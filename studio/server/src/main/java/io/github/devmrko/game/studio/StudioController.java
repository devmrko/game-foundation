package io.github.devmrko.game.studio;

import io.github.devmrko.foundation.jobs.JobEngine;
import io.github.devmrko.foundation.jobs.Job;
import org.springframework.web.bind.annotation.*;
import org.springframework.http.*;
import org.springframework.core.io.FileSystemResource;
import org.springframework.web.server.ResponseStatusException;
import java.nio.file.*;
import java.util.*;

@RestController
@RequestMapping("/api")
public class StudioController {
    private final Documents docs;private final Assets assets;private final ImageProvider images;private final JobEngine jobs;
    private final int allowance=Integer.parseInt(System.getenv().getOrDefault("STUDIO_GENERATION_LIMIT","8"));
    StudioController(Documents docs,Assets assets,ImageProvider images,JobEngine jobs){this.docs=docs;this.assets=assets;this.images=images;this.jobs=jobs;}
    @GetMapping("/capabilities") Map<String,Object> capabilities(){
        return Map.of("image",Map.of("connected",images.configured(),"provider",images.provider,"model",images.model,"edit",true,"limit",allowance),
            "model3d",Map.of("connected",false,"provider","Meshy","reason","3D 생성 어댑터 연결 전"),
            "story",Map.of("connected",false,"reason","이야기 자연어 생성 연결 전"),"localOnly",true);
    }
    @GetMapping("/projects") List<Map<String,Object>> projects(){return docs.list("project","");}
    @PostMapping("/projects") Map<String,Object> create(@RequestBody Map<String,Object> body)throws Exception{
        String name=Documents.text(body,"name",80),genre=Documents.text(body,"genre",30);
        if(!Set.of("story2d","gomoku","sports3d").contains(genre))throw bad("지원하는 장르를 골라 주세요.");
        var project=new LinkedHashMap<String,Object>();project.put("name",name);project.put("genre",genre);
        project.put("style",body.getOrDefault("style","따뜻한 색의 손그림 게임 일러스트, 일관된 캐릭터 비율"));
        project.put("slots",Map.of());
        project.put("story",narrativeStory(docs.decode(Files.readString(Path.of("addons/game_foundation/creation/samples/story.json")))));
        return docs.create("project","",project);
    }
    @GetMapping("/projects/{id}") Map<String,Object> project(@PathVariable String id){return docs.get(id,"project");}
    @GetMapping("/projects/{id}/draft/{scope}") Map<String,Object> draft(@PathVariable String id,@PathVariable String scope){
        docs.get(id,"project");draftScope(scope);return docs.draft(id,scope);
    }
    @PutMapping("/projects/{id}/draft/{scope}") Map<String,Object> draft(@PathVariable String id,@PathVariable String scope,@RequestBody Map<String,Object> body){
        docs.get(id,"project");draftScope(scope);
        if(docs.encode(body).length()>6000)throw bad("초안 길이를 확인해 주세요.");
        return docs.saveDraft(id,scope,body);
    }
    private void draftScope(String scope){if(!Set.of("character2d","world2d").contains(scope))throw bad("소재 종류를 확인해 주세요.");}
    @PutMapping("/projects/{id}") Map<String,Object> save(@PathVariable String id,@RequestBody Map<String,Object> body){
        var current=docs.get(id,"project");
        current.put("name",Documents.text(body,"name",80));current.put("style",Documents.text(body,"style",1200));
        return docs.replace(id,"project",Documents.revision(body),current);
    }
    @PostMapping("/projects/{id}/copy") Map<String,Object> copy(@PathVariable String id){
        var data=docs.get(id,"project");data.remove("id");data.remove("revision");data.put("name",data.get("name")+" 복사");
        return docs.create("project","",data);
    }
    @GetMapping("/assets") List<Map<String,Object>> assetList(@RequestParam(defaultValue="")String project){return docs.list("asset",project);}
    @GetMapping(value="/assets/{id}/image",produces=MediaType.IMAGE_PNG_VALUE) FileSystemResource image(@PathVariable String id){return new FileSystemResource(assets.path(id));}
    @PostMapping("/projects/{project}/import") Map<String,Object> upload(@PathVariable String project,@RequestBody Map<String,Object> body)throws Exception{
        docs.get(project,"project");String kind=kind(body),name=Documents.text(body,"name",80),data=Documents.text(body,"data",23_000_000);
        return assets.publish(project,kind,name,"이미지 가져오기","",Base64.getDecoder().decode(data),"사용자 가져오기 / "+Documents.text(body,"source",600));
    }
    @PostMapping("/projects/{project}/apply") Map<String,Object> apply(@PathVariable String project,@RequestBody Map<String,Object> body){
        var data=docs.get(project,"project");String role=Documents.text(body,"role",30),asset=Documents.text(body,"assetId",64);
        if(!Set.of("player","guide","archivist","field","lookout").contains(role))throw bad("적용할 역할을 골라 주세요.");
        if(!"story2d".equals(data.get("genre")))throw bad("현재 이미지 적용은 2D 이야기 키트에서 지원합니다.");
        assets.compatible(asset,project,Set.of("player","guide","archivist").contains(role)?"character2d":"world2d");
        @SuppressWarnings("unchecked") var slots=new LinkedHashMap<String,Object>((Map<String,Object>)data.get("slots"));
        slots.put(role,asset);data.put("slots",slots);
        return docs.replace(project,"project",Documents.revision(body),data);
    }
    @PostMapping("/projects/{project}/generate") synchronized Map<String,Object> generate(@PathVariable String project,@RequestBody Map<String,Object> body){
        var data=docs.get(project,"project");String prompt=Documents.text(body,"prompt",2500),kind=kind(body),name=Documents.text(body,"name",80);
        String key=Documents.text(body,"key",80),parent=(String)body.getOrDefault("parentId","");
        String combined=prompt+"\nProject art direction: "+data.get("style");
        var previous=docs.list("generation",project);
        var found=previous.stream().filter(v->key.equals(v.get("key"))).findFirst();
        if(found.isPresent()){
            var item=found.get();
            if(!Objects.equals(item.get("prompt"),combined)||!Objects.equals(item.get("kind"),kind)||!Objects.equals(item.get("parentId"),parent)||!Objects.equals(item.get("name"),name))throw new ResponseStatusException(HttpStatus.CONFLICT);
            return queued(item);
        }
        if(!images.configured())throw new ResponseStatusException(HttpStatus.SERVICE_UNAVAILABLE,"PROVIDER_NOT_CONFIGURED");
        if(previous.size()>=allowance)throw new ResponseStatusException(HttpStatus.TOO_MANY_REQUESTS,"GENERATION_LIMIT");
        if(!parent.isEmpty())assets.compatible(parent,project,kind);
        var request=new LinkedHashMap<String,Object>();request.put("projectId",project);request.put("prompt",combined);request.put("kind",kind);
        request.put("name",name);request.put("key",key);request.put("parentId",parent);request.put("outcome","QUEUED");
        var saved=docs.create("generation",project,request);return queued(saved);
    }
    private Map<String,Object> queued(Map<String,Object> request){
        Job job=jobs.submit("studio-image",(String)request.get("id"),"image:"+request.get("projectId")+":"+request.get("key"));
        return Map.of("id",job.id(),"requestId",request.get("id"),"status",job.status());
    }
    @GetMapping("/projects/{project}/jobs") List<Map<String,Object>> generationList(@PathVariable String project){
        docs.get(project,"project");var versions=docs.list("asset",project);
        return docs.list("generation",project).stream().map(item->{
            Map<String,Object> result=new LinkedHashMap<>(item);result.put("requestId",item.get("id"));result.putAll(docs.job((String)item.get("id")));
            if(!result.containsKey("assetId"))versions.stream().filter(a->item.get("id").equals(a.get("requestId"))).findFirst().ifPresent(a->{
                result.put("assetId",a.get("id"));result.put("outcome","RECOVERED");
            });
            return result;
        }).toList();
    }
    @PostMapping("/jobs/{id}/cancel") Map<String,Object> cancel(@PathVariable UUID id){
        Job job=jobs.find(id).orElseThrow(()->new ResponseStatusException(HttpStatus.NOT_FOUND));
        boolean cancelled=jobs.cancelQueued(id);
        return Map.of("cancelled",cancelled,"status",cancelled?"CANCELLED":job.status(),"message",cancelled?"대기 중 작업을 취소했습니다.":"이미 접수된 생성은 원격 취소를 지원하지 않습니다. 결과가 자동 적용되지는 않습니다.");
    }
    @GetMapping("/runtime/{id}") Map<String,Object> runtime(@PathVariable String id){
        var project=docs.get(id,"project");
        @SuppressWarnings("unchecked") var slots=(Map<String,Object>)project.get("slots");
        var urls=new LinkedHashMap<String,Object>();slots.forEach((role,asset)->urls.put(role,"/api/assets/"+asset+"/image"));
        @SuppressWarnings("unchecked") var story=(Map<String,Object>)project.get("story");
        return Map.of("id",id,"title",project.get("name"),"story",narrativeStory(story),"images",urls,"revision",project.get("revision"));
    }
    @SuppressWarnings("unchecked") static Map<String,Object> narrativeStory(Map<String,Object> story){
        var scenes=(Map<String,Map<String,Object>>)story.get("scenes");
        if(scenes!=null&&scenes.containsKey("field"))scenes.get("field").put("objective","안내자 가까이에서 상호작용해 편지를 받고, 오른쪽 출구로 이동하세요.");
        var dialogues=(Map<String,Map<String,Object>>)story.get("dialogues");
        if(dialogues!=null&&dialogues.containsKey("accepted"))dialogues.get("accepted").put("text","고맙습니다. 대화를 마친 뒤 오른쪽 파란 출구 가까이에서 상호작용하면 전망대로 이동합니다.");
        return story;
    }
    @GetMapping("/fonts/korean") FileSystemResource font(){return new FileSystemResource(Path.of("addons/game_foundation/fonts/NotoSansKR.ttf"));}
    @PostMapping("/projects/{id}/export") Map<String,Object> export(@PathVariable String id)throws Exception{
        Path file=new ProjectExport(docs,assets).export(id);return Map.of("url","/api/exports/"+file.getFileName());
    }
    @GetMapping("/exports/{name}") ResponseEntity<FileSystemResource> archive(@PathVariable String name){
        if(!name.matches("[a-f0-9-]{36}\\.zip"))throw bad("내보낸 파일을 찾을 수 없습니다.");
        return ResponseEntity.ok().header(HttpHeaders.CONTENT_DISPOSITION,"attachment; filename=game-project.zip")
            .contentType(MediaType.APPLICATION_OCTET_STREAM).body(new FileSystemResource(Path.of("build/studio/exports",name)));
    }
    static String kind(Map<String,Object> body){String value=Documents.text(body,"kind",30);if(!Set.of("character2d","world2d").contains(value))throw bad("지원하는 소재 종류를 골라 주세요.");return value;}
    static ResponseStatusException bad(String message){return new ResponseStatusException(HttpStatus.BAD_REQUEST,message);}
}
