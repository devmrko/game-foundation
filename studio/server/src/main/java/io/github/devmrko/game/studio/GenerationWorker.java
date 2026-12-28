package io.github.devmrko.game.studio;

import io.github.devmrko.foundation.jobs.JobHandler;
import org.springframework.stereotype.Component;
import org.springframework.web.client.HttpStatusCodeException;
import org.springframework.web.client.ResourceAccessException;
import java.util.*;

@Component
public class GenerationWorker implements JobHandler {
    final Documents docs; final ImageProvider images; final Assets assets;
    GenerationWorker(Documents docs,ImageProvider images,Assets assets){this.docs=docs;this.images=images;this.assets=assets;}
    public String type(){return "studio-image";}
    // No automatic replay: a timed out provider request may already have incurred a charge.
    public String handle(String id)throws Exception{
        var request=docs.get(id,"generation");
        String parent=(String)request.get("parentId");
        try{
            byte[] input=parent.isEmpty()?null:assets.bytes(parent);
            var bytes=images.generate((String)request.get("prompt"),(String)request.get("kind"),input);
            var version=assets.publish((String)request.get("projectId"),(String)request.get("kind"),(String)request.get("name"),
                (String)request.get("prompt"),parent,bytes,images.provider+" / "+images.model,id);
            request.put("assetId",version.get("id"));request.put("outcome","SUCCEEDED");
            docs.replace(id,"generation",Documents.revision(request),request);
            return (String)version.get("id");
        }catch(Exception failure){
            // Do not expose raw provider messages or send uncertain requests again.
            String code=failure instanceof ResourceAccessException?"OUTCOME_UNKNOWN":failure instanceof HttpStatusCodeException?"PROVIDER_REJECTED":"GENERATION_FAILED";
            request.put("outcome",code);docs.replace(id,"generation",Documents.revision(request),request);throw failure;
        }
    }
}
