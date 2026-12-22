package io.github.devmrko.game.studio;

import java.awt.image.BufferedImage;
import java.io.*;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;
import javax.imageio.ImageIO;
import org.springframework.stereotype.Service;
import org.springframework.http.HttpStatus;
import org.springframework.web.server.ResponseStatusException;
import org.springframework.beans.factory.annotation.Autowired;

@Service
public class Assets {
    private final Documents docs;
    final Path directory;
    @Autowired Assets(Documents docs)throws IOException{this(docs,Path.of("build/studio/blobs").toAbsolutePath());}
    Assets(Documents docs,Path directory)throws IOException{this.docs=docs;this.directory=directory;Files.createDirectories(directory);}
    public Map<String,Object> publish(String project,String kind,String name,String prompt,String parent,byte[] bytes,String origin)throws Exception{
        return publish(project,kind,name,prompt,parent,bytes,origin,"");
    }
    public Map<String,Object> publish(String project,String kind,String name,String prompt,String parent,byte[] bytes,String origin,String requestId)throws Exception{
        if(bytes.length>16_000_000)throw new ResponseStatusException(HttpStatus.BAD_REQUEST,"이미지는 16MB 이하여야 합니다.");
        BufferedImage image;
        try(var input=ImageIO.createImageInputStream(new ByteArrayInputStream(bytes))){
            var readers=ImageIO.getImageReaders(input);
            if(!readers.hasNext())throw new ResponseStatusException(HttpStatus.BAD_REQUEST,"PNG 또는 JPEG 이미지를 골라 주세요.");
            var reader=readers.next();
            try{
                reader.setInput(input);
                if(!Set.of("png","jpeg","jpg").contains(reader.getFormatName().toLowerCase(Locale.ROOT))||reader.getWidth(0)>4096||reader.getHeight(0)>4096)
                    throw new ResponseStatusException(HttpStatus.BAD_REQUEST,"4096px 이하 PNG 또는 JPEG 이미지를 골라 주세요.");
                image=reader.read(0);
            }finally{reader.dispose();}
        }
        // Re-encode as PNG: never retain arbitrary uploaded executable/metadata content.
        var output=new ByteArrayOutputStream();ImageIO.write(image,"png",output);bytes=output.toByteArray();
        String hash=HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(bytes));
        Path staging=Files.createTempFile(directory,"stage-",".png");
        try{Files.write(staging,bytes);Files.move(staging,directory.resolve(hash+".png"),StandardCopyOption.REPLACE_EXISTING,StandardCopyOption.ATOMIC_MOVE);}
        finally{Files.deleteIfExists(staging);}
        var body=new LinkedHashMap<String,Object>();
        body.put("projectId",project);body.put("kind",kind);body.put("name",name);body.put("prompt",prompt);
        body.put("parentId",parent==null?"":parent);body.put("blob",hash);body.put("width",image.getWidth());body.put("height",image.getHeight());
        body.put("origin",origin);body.put("status","READY");body.put("usage",kind.equals("character2d")?"static-character":"scene-background");
        body.put("requestId",requestId);
        body.put("hasAlpha",image.getColorModel().hasAlpha());
        return docs.create("asset",project,body);
    }
    byte[] bytes(String id)throws IOException{return Files.readAllBytes(path(id));}
    Path path(String id){var asset=docs.get(id,"asset");String hash=(String)asset.get("blob");return directory.resolve(hash+".png");}
    void compatible(String id,String project,String kind){
        var asset=docs.get(id,"asset");
        if(!asset.get("kind").equals(kind)||!asset.get("status").equals("READY"))throw new ResponseStatusException(HttpStatus.BAD_REQUEST,"이 역할에 적용할 수 없는 소재입니다.");
        // The local author may explicitly reuse an immutable version from another project.
    }
}
